FROM fluent/fluentd:edge-debian
USER root

# To connect to docker.elastic.co/elasticsearch/elasticsearch:8.x, it requires elasticsearch v8 gem
# Ref. https://github.com/elastic/elasticsearch-ruby/blob/main/README.md#compatibility
RUN gem install --no-document \
        elasticsearch:8.19.0 \
        fluent-plugin-elasticsearch:5.4.3 \
 && gem sources --clear-all \
 && rm -rf "$(gem env gemdir)"/cache/*.gem /tmp/* /var/tmp/*

USER fluent